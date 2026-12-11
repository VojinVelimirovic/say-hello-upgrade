import { useEffect, useState } from 'react';
import { useAllUsersBySenderId } from '../user/hooks/useAllUsersBySenderId';
import SearchBar from '../../ui/SearchBar';
import QuickActions from './QuickActions';
import FriendChatCard from './FriendChatCard';
import AddFriend from './AddFriend';
import AddFriendCard from './AddFriendCard';
import { useChat } from '../../context/UserContext';
import LoadingChattingCards from '../../ui/LoadingChatingCards';
import { useGroup } from '../../context/GroupContext';

export function Connections() {
  const { user, showUsers, activeView, refetchChats, updatedPartnerOperations, usersToShow } = useChat();
  const { mutate, isLoading, error, AllUsers: AllUsersBySenderId } = useAllUsersBySenderId();
  const {GroupJoinedOrLeft} =useGroup();
  const [filteredUsers, setFilteredUsers] = useState(AllUsersBySenderId); 

  const handleSearch = (query) => {
    if (!query.trim()) {
      setFilteredUsers(showUsers ? usersToShow : AllUsersBySenderId);
    } else {
      const filtered = showUsers ?
        usersToShow ?.filter((user) =>
        user.username.toLowerCase().includes(query.toLowerCase()))
      : 
      AllUsersBySenderId ?.filter((user) =>
        user.chatPartnerName.toLowerCase().includes(query.toLowerCase()) )
      ;
      setFilteredUsers(filtered);
    }
  };

  useEffect(() => {
    if (user?.userId) {
      mutate(user.userId);
    }
  }, [mutate, user?.userId, refetchChats, updatedPartnerOperations]);

  useEffect(() => {
    setFilteredUsers(showUsers ? usersToShow : AllUsersBySenderId);
  }, [showUsers, usersToShow, AllUsersBySenderId ,GroupJoinedOrLeft]);

  return (
    <div className="bg-[#f8fafc] flex flex-col h-full min-h-0">
      <QuickActions/>
      <AddFriend />
      <SearchBar onSearch={handleSearch} />

      {isLoading && <LoadingChattingCards/>}
      {error && <p>Error fetching messages: {error.message}</p>}
      {showUsers && filteredUsers?.length === 0 && (
        <p className="text-center text-lightText mt-10">{EMPTY_MESSAGES[activeView]}</p>
      )}

      <div className="flex-1 min-h-0 overflow-y-auto relative mb-10">
        {filteredUsers?.map((user) =>
          showUsers ? (
            <AddFriendCard key={user.userId} user={user} />
          ) : (
            <FriendChatCard key={user.chatPartnerId} chatInfo={user} />
          )
        )}
      </div>
    </div>
  );
}

const EMPTY_MESSAGES = {
  archived: "No archived chats.",
  blocked: "No blocked users.",
  groups: "You are not in any groups yet.",
  allUsers: "No users found.",
};

export default Connections;
